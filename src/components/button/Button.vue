<template>
  <a-button v-bind="buttonAttr" :size="props.size">
    <span class="">
      {{ props.text }}
    </span>
  </a-button>
</template>

<script setup lang="ts">
import { computed } from 'vue';

// 用于 props 接收的类型
type ButtonType = AButtonType | ColorType

// a-button 支持的 type 类型
type AButtonType = 'primary' | 'dashed' | 'text' | 'link'

// 用于改变颜色的类型 需要手动处理
type ColorType = 'success' | 'warning' | 'danger' | 'info' | 'default'

// 尺寸
type SizeType = 'large' | 'default' | 'small'

const props = withDefaults(defineProps<{
  type?: ButtonType,
  text?: string,
  size?: SizeType,
}>(), {
  type: 'primary',
  text: '按钮',
  size: 'default',
})

const buttonAttr = computed(() => {
  switch (props.size) {
    case 'small':

  }

  switch (props.type) {

    // a-button 自带的类型
    case 'primary':
    case 'dashed':
    case 'text':
    case 'link':
      return {
        type: props.type
      }

    // 自定义颜色  通过指定 background-color 来设置  记得同步 color 颜色  记得添加 !
    case 'success':
      return {
        type: 'default',
        class: `
          bg-bgSuccess!
          text-SuccessText!
          border-successBorder!

          hover:bg-successBgHover!
          hover:text-SuccessTextHover!
          hover:border-successBorderHover!

          active:bg-successBgActive!
          active:text-SuccessTextActive!
          active:border-successBorderActive!
        `
      }
    case 'warning':
      return {
        type: 'default',
        class: `
          bg-bgwarning!
          text-warningText!
          border-warningBorder!

          hover:bg-warningBgHover!
          hover:text-warningTextHover!
          hover:border-warningBorderHover!

          active:bg-warningBgActive!
          active:text-warningTextActive!
          active:border-warningBorderActive!
        `
      }
    case 'info':
      return {
        type: 'default',
        class: `
          bg-primary!
          text-textInverse!
        `
      }

    // a-button 的危险按钮样式
    case 'danger':
      return {
        type: 'default',
        danger: true
      }

    // 默认
    case 'default':
    default:
      return {
        type: 'default'
      }
  }
})

</script>
